using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// What the player must not miss (57-played-by-hand, points 2 and 4): a mark at the edge for every ship he sees and that the picture does not show, the stop at the first contact, and how badly each enemy is hurt.
public partial class SpaceCommand
{
    // ---------------------------------------------------------------- marks at the edge

    readonly List<(int Ship, Vector2 At, Vector2 Way, Rect2 Box)> _edge = new(); int _edgeOver = -1; const float Inset = 26, Head = 13; // at 810 high
    /// <summary>For the checks and whoever plays: the marks that stand at the edge now.</summary>
    public IEnumerable<(int Ship, Vector2 At, Rect2 Box)> EdgeMarks => _edge.Select(e => (e.Ship, e.At, e.Box)); public bool Shows(Vector3 at) => Open(at);
    /// <summary>For the checks: the circle of a ship so long at this place is in the picture and under nothing that is written.</summary>
    public bool Holds(Vector3 at, float length) { float slant = Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)), w = length * RingWide / Pixel(); var half = new Vector2(w, w * slant); var box = new Rect2(Screen(at) - half, half * 2); return new Rect2(Vector2.Zero, GetViewportRect().Size).Encloses(box) && !Taken().Any(t => t.Intersects(box)); }
    public bool Whole(int ship) => Holds(_s.Ships[ship].Node.Position, _s.Ships[ship].Long); /* the hull without its ring */ public bool HullFree(int ship) => Holds(_s.Ships[ship].Node.Position, _s.Ships[ship].Long * 0.5f / RingWide); /* four fifths of it */ public bool MostlyFree(int ship) => Holds(_s.Ships[ship].Node.Position, _s.Ships[ship].Long * 0.5f / RingWide * MostOfIt);

    /// <summary>Where the picture is free: what is written or pressed lies over the rest.</summary>
    IEnumerable<Rect2> Taken() => Places(false);
    /// <summary>The place of every part of the screen. The enemy's, and the line over the buttons, count also while nothing stands there: they come up under the pointer, and a mark or a name must not jump away from it then. all: those too that are not up yet.</summary>
    IEnumerable<Rect2> Places(bool all)
    {
        var size = Wide; if (_panes.Length == 0) yield break; if (_fleet.On) yield return _fleet.Box; else if (all) yield return new Rect2(0, size.Y - 24 - WaitHigh - _numbered.Length * (RowHigh + RowGap) - RowTwo, FleetWide, 24 + WaitHigh + _numbered.Length * (RowHigh + RowGap) + RowTwo); if (_ship.On) yield return _ship.Box; else if (all) yield return new Rect2(size.X - ShipWide, size.Y - ShipHigh, ShipWide, ShipHigh);
        float bar = AsksRest ? 146 : _dying.Length > 0 ? 102 + HalfHigh : 102; /* two lines while it stands for a dying ship */ if (_orderBar.On) yield return _orderBar.Box.Merge(new Rect2(size.X / 2 - 300, size.Y - bar, 600, bar)); else if (all) yield return new Rect2(size.X / 2 - 300, size.Y - bar, 600, bar); /* ten buttons for a ship that can do everything */ if (_balance.On || all) yield return new Rect2(_balance.On ? _balance.Box.Position : new Vector2(size.X / 2 - 200, 6), _balance.On ? _balance.Box.Size : new Vector2(400, 38)); if (_underClock.Size.Y > 0) yield return _underClock; yield return new Rect2(size.X - 350, 8, 342, 104); if (_newsBox.Size.Y > 0) yield return _newsBox;
    }

    readonly Dictionary<int, float> _fell = new(); const float FellStays = 8; // the ships that died where the picture did not show them, and when; seconds their mark stays
    /// <summary>For the check: these ships, what stands on a mark, and the lines of news with their ships.</summary>
    public IReadOnlyDictionary<int, float> Fell => _fell; public string WordsOn(int ship) => MarkWords(ship); public IEnumerable<(int Ship, Rect2 Box)> NewsLines => _newsRows;
    /// <summary>Where a ship is as far as the player knows: one out of sight, where it was seen last.</summary>
    Vector3 Known(int ship) => _view.Ship(ship) == null && _view.Marks.FirstOrDefault(m => m.Id == ship) is { } mark ? Place(mark.Motion) : _s.Ships[ship].Flight.Place(_clock);
    /// <summary>For the check: where a ship would stand now if the camera were still there.</summary>
    public Vector2 SeenFrom(Vector3 look, float across, int ship) => From(across, _eye.Turn).See(look, _s.Ships[ship].Flight.Place(_clock) with { Y = 0 });
    /// <summary>Any part of its ring, or of what lies inside it, is in the picture and not under the list or the panel (64-played-a-third-time, point 4).</summary>
    public bool InPicture(int ship)
    {
        var at = Lifted(ship); if (Shown(OnScreen(at))) return true; float r = _s.Ships[ship].Long * RingWide;
        for (int i = 0; i < 72; i++) { float a = i * Mathf.Tau / 72; var way = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * r; if (Shown(OnScreen(at + way)) || i % 3 == 0 && Shown(OnScreen(at + way * 0.5f))) return true; } return false; // every five degrees: a sliver of the ring in the corner of the picture is enough
    }
    /// <summary>Where the ship is drawn: over the point the rules mean when it passes over a friend (order 124). Its ring, its marks and its lines are there too; goals stay on the plane.</summary>
    Vector3 Lifted(int ship) => _s.Ships[ship].Flight.Place(_clock) with { Y = _s.Ships[ship].Node.Position.Y };
    /// <summary>For the check: a panel lies over this place of the picture.</summary>
    public bool UnderPanel(Vector2 p) => Hides(p);
    /// <summary>For the check: whose mark the engines at this "?" may be, or -1.</summary>
    public int Thought(Rules.Contact c) => Perhaps(c) is { } who ? MarkOf(who.Id) : -1;
    public const float RingWide = 0.6f; // of a ship's length: how far its ring stands from its middle
    bool Shown(Vector2 p) => new Rect2(Vector2.Zero, GetViewportRect().Size).HasPoint(p) && !Hides(p);
    /// <summary>The list or the panel lies over this place.</summary>
    bool Hides(Vector2 p) => OnPane(p);
    readonly Dictionary<int, int> _goWith = new(); const float SideBySide = 180, Together1 = 2500, SameTime = 10; // enemies that leave beside another one of their class, and which one has the mark for both; points of the screen, metres, seconds
    /// <summary>For the check: the ship whose mark speaks for this one too, or itself.</summary>
    public int MarkOf(int ship) => _goWith.GetValueOrDefault(ship, ship);
    /// <summary>Two of a class that leave side by side at the same time have one mark, "2 Wasps, leave in about 105 s": the same words twice read like a mistake (the Pursuit lead, 25 December). Once together, they part only when they are half as far again from each other.</summary>
    void GoTogether(Func<int, Vector2> ideal)
    {
        var was = new Dictionary<int, int>(_goWith); _goWith.Clear(); var those = _view.Ships.Where(s => s.Side != Side && s.Leaving && !InPicture(s.Id)).OrderBy(s => s.Id).Select(s => (s.Id, s.Class.Name, Goes: Goes(s.Id), At: Place(s.Motion), On: ideal(s.Id))).Where(s => s.Goes is { Kept: false, Edge: false, Counts: false } g && !float.IsNaN(g.Seconds)).ToArray();
        for (int i = 1; i < those.Length; i++) for (int j = 0; j < i; j++)
        {
            var (a, b) = (those[j], those[i]); float much = was.TryGetValue(b.Id, out int lead) && lead == a.Id ? 1.5f : 1; if (_goWith.ContainsKey(a.Id) || a.Name != b.Name || Math.Abs(a.Goes.Value.Seconds - b.Goes.Value.Seconds) > SameTime * much || a.At.DistanceTo(b.At) > Together1 * much || a.On.DistanceTo(b.On) > SideBySide * Tall * much) continue; _goWith[b.Id] = a.Id; break;
        }
        var gone = _view.Marks.Where(Slips).OrderBy(m => m.Id).ToArray(); for (int i = 1; i < gone.Length; i++) for (int j = 0; j < i; j++) if (!_goWith.ContainsKey(gone[j].Id) && gone[j].Class.Name == gone[i].Class.Name && Place(gone[j].Motion).DistanceTo(Place(gone[i].Motion)) < OnePlace) { _goWith[gone[i].Id] = gone[j].Id; break; }
    }
    /// <summary>Where the arrow of this one leads: for those who have slipped out of the picture to the "?" of their engines, as long as there are any. It led to where the Wasps had come out twenty seconds ago, and nobody was there (the critic of 28 December). When that "?" stands in the picture there is no arrow: it is the answer itself.</summary>
    Vector3 Leads(int ship)
    {
        if (LostAt(ship) is not { } m || !Slips(m)) return Known(ship); var there = _view.Contacts.Where(c => Perhaps(c) is { } who && MarkOf(who.Id) == ship).Select(At).ToArray(); if (there.Length == 0) return Known(ship); var mid = there.Aggregate(Vector3.Zero, (a, b) => a + b) / there.Length; return there.MinBy(p => p.DistanceTo(mid)); // of several to the one in the middle, and never to the empty place between two of them
    }
    public Vector3 LeadsTo(int ship) => Leads(ship);
    /// <summary>He has seen it come out of the Deep, nobody sees it now, and the picture in which the battle stands does not show the place: an arrow at the edge says that it is still out there. The first fight stopped for the Rake and its five Wasps dropped out of the picture behind the Mandate without a trace (the critic of 28 December).</summary>
    bool Slips(Rules.MarkView m) => _host.Paused && !Watching && JustCame(m) > 0 && !CameNow(m.Id) && !Shown(OnScreen(Place(m.Motion)));
    string MarkWords(int ship) => LostAt(ship) is { } mark && InDock(mark) ? $"The {mark.Class.Name} lies there" : LostAt(ship) is { } gone && Slips(gone) ? $"{Counted(Enumerable.Repeat(gone.Class.Name, 1 + _goWith.Values.Count(s => s == ship)))}, out of sight" : (ship = MarkOf(ship)) >= 0 && _goWith.Values.Count(s => s == ship) is > 0 and int more && Goes(ship) is { } both ? $"{Counted(Enumerable.Repeat(_log.Ships[ship].Class, more + 1))}, {char.ToLowerInvariant(both.Words[0])}{both.Words[1..].Replace("eaves", "eave")}" : _log.Ships[ship].Class + (CameNow(ship) ? ", out of the Deep" : _view.Ship(ship) != null ? Goes(ship) is { } going ? $", {char.ToLowerInvariant(going.Words[0])}{going.Words[1..]}" : "" : Yours(ship) ? " lost" : " destroyed");

    /// <summary>Every ship in sight that lies outside the picture, or under the list or the panel, and for a while every one that died there, has an arrowhead with its name at the nearest free place of the edge.</summary>
    void EdgeOf()
    {
        var stood = _edge.ToArray(); _edge.Clear(); _placeMark = default; if (Over || _page != null || Opening || _films) { _goWith.Clear(); return; } var size = GetViewportRect().Size; float k = Tall, wide = Inset * k; var frame = new Rect2(Vector2.Zero, size).Grow(-wide); var blocks = Taken().Append(FoeRoom).Concat(_face is { On: true } ? [_face.Box] : Array.Empty<Rect2>()).ToArray(); var taken = blocks.Select(r => r.Grow(wide * 0.8f)).ToArray(); var mid = size / 2; var f = Ui.WinFace; int letters = Mathf.RoundToInt(Letters * k); GoTogether(id => Ideal(id).At); var hulls = !_host.Paused ? [] : _view.Ships.Where(s => InPicture(s.Id)).Select(s => { var p = OnScreen(Lifted(s.Id)); float half = _s.Ships[s.Id].Long * 0.4f / Pixel(); return new Rect2(p.X - half, p.Y - half * 0.7f, half * 2, half * 1.4f); }).ToArray();
        var lay = Array.Find(stood, e => _rightMark >= 0 ? e.Ship == _rightMark : e.Box.HasPoint(_mouse)); int held = lay.Box.HasArea() ? lay.Ship : -1; /* the one under the pointer stands still as long as it lies there, unless its ship has gone far round: nobody clicks at what jumps, and no other one takes its place */ if (held != _heldAt.Ship) _heldAt = (-1, default);
        foreach (int id in _view.Ships.OrderByDescending(s => s.Side != Side && s.Leaving).ThenByDescending(s => IsBeaten(s.Id)).Select(s => s.Id).Concat(_view.Marks.Where(m => InDock(m) || CameNow(m.Id) || Slips(m)).Select(m => m.Id)).Concat(_fell.Where(g => _clock - g.Value < FellStays && _view.Ship(g.Key) == null && LostAt(g.Key) == null).Select(g => g.Key)).OrderByDescending(id => id == held)) /* also one that nobody sees: the Ark out of the Deep made way for a Writ in the moment the pointer reached it (the check behind part=came) */
        {
            var place = Leads(id); var on = OnScreen(place); if (_goWith.ContainsKey(id) || (_view.Ship(id) == null && LostAt(id) != null ? Shown(on) : InPicture(id))) continue; var (ideal, way) = Ideal(id);
            Vector2 best = ideal; float least = 1e9f; Rect2 box = default; var name = MarkWords(id); float text = SpacePane.Wide(name, letters) + (IsAbout(id) ? AboutWide : 0);
            if (id == held && _heldAt.Ship != id) _heldAt = (id, ideal); bool stays = id == held && _heldAt.Ideal.DistanceTo(ideal) < 300 * k; /* how far its ship has gone round since the hand came, not how far the mark lies from its best place: where many stand at the edge that is further from the start, and it jumped */ foreach (var p in stays ? Round(ideal).Prepend(lay.At) : Round(ideal)) { float off = stays && p == lay.At ? -1 : p.DistanceTo(ideal); if (off >= least) continue; var b = Box(p, text); if (off >= 0 && _nameBoxes.Any(o => o.Intersects(b))) off += 4000; if (off >= 0 && hulls.Any(o => o.Intersects(b))) off += 300 * k; /* further along the edge rather than on somebody's hull, as long as the battle stands: while the ships move the marks would jump from under the hand */ if (off >= least) continue; if (taken.Any(r => r.HasPoint(p)) || blocks.Any(r => r.Intersects(b)) || _edge.Any(e => e.Box.Grow(4 * k).Intersects(b))) continue; (best, least, box) = (p, off, b); }
            if (least < 1e9f) _edge.Add((id, best, (on - best).LengthSquared() > 4 ? (on - best).Normalized() : way, box));
        }
        // the place the fight is about, while its name lies outside the picture or under a list
        if (Duty?.Place is { } goal && OnScreen(PlaceName(goal)) + new Vector2(0, _below) /* where its name stands now: it had slipped into the picture and stood there twice */ is var there && (!Shown(there) || Taken().Any(r => r.HasPoint(there))))
        {
            var (ideal, way) = IdealOf(there); float text = SpacePane.Wide(_aboutPlace, letters) + AboutWide, least = 1e9f; foreach (var p in Round(ideal)) { float off = p.DistanceTo(ideal); if (off >= least) continue; var b = Box(p, text); if (_nameBoxes.Any(o => o.Intersects(b))) off += 4000; if (off >= least || taken.Any(r => r.HasPoint(p)) || blocks.Any(r => r.Intersects(b)) || _edge.Any(e => e.Box.Grow(4 * k).Intersects(b))) continue; least = off; _placeMark = (p, (there - p).LengthSquared() > 4 ? (there - p).Normalized() : way, b); }
        }
        // a mark that has made way for a picture or a list still counts for a moment where it stood: somebody may be about to click it
        _moved.RemoveAll(m => _real - m.At > MarkStays); foreach (var e in stood) if (_edge.FindIndex(n => n.Ship == e.Ship) is var now && (now < 0 || !_edge[now].Box.Intersects(e.Box))) _moved.Add((e.Ship, e.Box.Grow(MarkRoom), _real));
        // along the line from the middle of the picture to the ship, as far out as the edge
        (Vector2 At, Vector2 Way) Ideal(int id) => IdealOf(OnScreen(Leads(id)));
        (Vector2 At, Vector2 Way) IdealOf(Vector2 on)
        {
            var way = (on - mid).Normalized(); float far = Math.Min(Math.Abs(way.X) < 1e-4f ? 1e9f : (way.X > 0 ? frame.End.X - mid.X : mid.X - frame.Position.X) / Math.Abs(way.X), Math.Abs(way.Y) < 1e-4f ? 1e9f : (way.Y > 0 ? frame.End.Y - mid.Y : mid.Y - frame.Position.Y) / Math.Abs(way.Y));
            return (frame.HasPoint(on) ? on : mid + way * far, way);
        }
        // the place itself, the picture's edge all round, and the edges of whatever lies in the way
        IEnumerable<Vector2> Round(Vector2 ideal)
        {
            yield return ideal; foreach (var r in taken.Append(frame)) { float step = 12 * k; for (float x = r.Position.X; x <= r.End.X; x += step) { yield return In(new Vector2(x, r.Position.Y - 1)); yield return In(new Vector2(x, r.End.Y + 1)); } for (float y = r.Position.Y; y <= r.End.Y; y += step) { yield return In(new Vector2(r.Position.X - 1, y)); yield return In(new Vector2(r.End.X + 1, y)); } yield return In(new Vector2(ideal.X, r.Position.Y - 1)); yield return In(new Vector2(ideal.X, r.End.Y + 1)); yield return In(new Vector2(r.Position.X - 1, ideal.Y)); yield return In(new Vector2(r.End.X + 1, ideal.Y)); }
        }
        Vector2 In(Vector2 p) => p.Clamp(frame.Position, frame.End);
        // arrowhead and name together: the name lies on the inner side
        Rect2 Box(Vector2 p, float text) { float h = Head * k; bool left = p.X < size.X * 0.5f; return new Rect2(left ? p.X - h : p.X + h - text - 3 * h, p.Y - h * 1.1f, text + 3 * h, 2.2f * h); }
    }

    (Vector2 At, Vector2 Way, Rect2 Box) _placeMark; /// <summary>For the check: the mark at the edge of the picture that shows the way to the place the fight is about; empty while its name is in the picture.</summary>
    public Rect2 PlaceMark => _placeMark.Box;
    /// <summary>The pointer is on it: a click brings the camera there, and an order given there goes to the place itself, not to what lies behind the mark.</summary>
    bool OnPlaceMark(Vector2 p) => _placeMark.Box.HasArea() && !Over && _page == null && _placeMark.Box.Grow(MarkRoom).HasPoint(p);

    /// <summary>In front of the camera: only of such a place the lens can say where it shows.</summary>
    bool InFront(Vector3 at) { var local = _s.Cam.GlobalTransform.AffineInverse() * at; return local.Z < local.Length() * -0.2f; }
    /// <summary>Where a place of the field lies on the screen, also far outside and behind the camera, where the lens gives no answer.</summary>
    Vector2 OnScreen(Vector3 at)
    {
        if (InFront(at)) return Screen(at); var size = GetViewportRect().Size; var d = at - _eye.Look; float turn = Mathf.DegToRad(_eye.Turn); return size / 2 + new Vector2(d.X * Mathf.Cos(turn) - d.Z * Mathf.Sin(turn), d.Z * Mathf.Cos(turn) + d.X * Mathf.Sin(turn)).Normalized() * size.Length() * 2;
    }

    /// <summary>The mark or the line of news under the pointer; a click on it brings the camera to its ship. The end of a way, its arrow and its waypoints go first: a hand that reaches for them means them.</summary>
    int EdgeAt(Vector2 p) { if (Over || _page != null) return -1; if (_balance?.At(p) is { Name: "ship" } icon) return Saw(icon.Of) ? icon.Of : -1; if (_newsRows.FindIndex(r => r.Ship >= 0 && r.Box.HasPoint(p)) is >= 0 and int line) return _newsRows[line].Ship; if (_edge.Count == 0 && _moved.Count == 0 && _real - _markWas.At > MarkStays || Hold(p).Grip != Grip.Box) return -1; int i = _edge.FindIndex(e => e.Box.Grow(MarkRoom).HasPoint(p)); if (i < 0) return _real - _markWas.At <= MarkStays && _markWas.Box.HasPoint(p) && Meant(_markWas.Ship) ? _markWas.Ship : _moved.FindLastIndex(m => _real - m.At <= MarkStays && m.Box.HasPoint(p) && Meant(m.Ship)) is >= 0 and int left ? _moved[left].Ship : -1; if (p == _mouse) _markWas = (_edge[i].Ship, _edge[i].Box.Grow(MarkRoom), _real); return _edge[i].Ship; }
    (int Ship, Vector2 Ideal) _heldAt = (-1, default); // the mark under the pointer, and where its best place was when the pointer came
    bool Meant(int ship) => ship >= 0 && (_view.Ship(ship) != null || LostAt(ship) != null);
    (int Ship, Rect2 Box, float At) _markWas = (-1, default, -9); const float MarkStays = 0.35f, MarkRoom = 6; /* points around it that count as well */ readonly List<(int Ship, Rect2 Box, float At)> _moved = new(); // a mark that goes or moves away in the moment of the click was still meant

    /// <summary>For the checks: the left button would take hold of a way's end, its arrow or a waypoint here.</summary>
    public bool Grips(Vector2 p) => Hold(p).Grip != Grip.Box;

    void DrawEdge(Overlay on)
    {
        float k = Tall, h = Head * k; int letters = Mathf.RoundToInt(Letters * k); foreach (var (ship, at, way, box) in _edge)
        {
            bool you = Yours(ship), over = ship == _edgeOver; var ink = you ? Ui.You : Orange; Arrow(at, way, box, ink, over);
            if (IsBeaten(ship)) BeatAt(on, at, way, h, ink); bool left = Math.Abs(box.Position.X - at.X + h) < 1; float from = left ? at.X + 1.5f * h : box.Position.X + 0.5f * h; if (IsAbout(ship)) { Stamp(on, About, new Vector2(from, at.Y - 4).Round(), ink, false); from += AboutWide; } on.DrawString(Ui.WinFace, new Vector2(from, at.Y + 8 * k).Round(), MarkWords(ship), HorizontalAlignment.Left, -1, letters, over ? Colors.White : HardlyHome(ship) ? Red : you ? Blue : ink);
        }
        if (_placeMark.Box.HasArea())
        {
            var (at, way, box) = _placeMark; bool over = !_overPanel && OnPlaceMark(_mouse), held = _view.TaskHeld.Ship >= 0; var ink = !held ? Grey1 : Yours(_view.TaskHeld.Ship) ? Blue : Orange; Arrow(at, way, box, ink, over); float from = Math.Abs(box.Position.X - at.X + h) < 1 ? at.X + 1.5f * h : box.Position.X + 0.5f * h;
            Stamp(on, About, new Vector2(from, at.Y - 4).Round(), ink, false); on.DrawString(Ui.WinFace, new Vector2(from + AboutWide, at.Y + 8 * k).Round(), _aboutPlace, HorizontalAlignment.Left, -1, letters, over ? Colors.White : ink);
        }
        void Arrow(Vector2 at, Vector2 way, Rect2 box, Color ink, bool over)
        {
            var side = new Vector2(-way.Y, way.X); on.DrawRect(box, new Color(Look.Bg, over ? 0.95f : 0.72f)); if (over) on.DrawRect(box, ink, false, 1);
            var tip = at + way * h * 1.05f; on.DrawColoredPolygon([tip, at - way * h * 0.95f + side * h * 0.5f, at - way * h * 0.45f], ink); on.DrawColoredPolygon([tip, at - way * h * 0.45f, at - way * h * 0.95f - side * h * 0.5f], ink); // twice as long as wide, with a notch in its back: it cannot be read as pointing sideways
        }
    }

    // ---------------------------------------------------------------- the first contact

    readonly Dictionary<int, float> _lastSeen = new(); readonly List<int> _justSeen = new(); float _justAt = -9; string _sightLine; readonly HashSet<string> _sighted = new(); /* every line that says who came into sight, not only the newest: the Barricade two seconds later had cut the reading of five others short (the critic of 27 December) */ bool _contact;
    /// <summary>The battle stops once by itself when the first enemy comes into sight. The checks and the films that know what comes switch it off.</summary>
    public bool StopsAtContact = true;

    /// <summary>An enemy comes into sight: news the first time, and again when nobody has seen it for twenty seconds. Several at once are one line.</summary>
    void Sighted(int ship, bool seen)
    {
        if (!seen) { _lastSeen[ship] = _clock; return; } bool before = _lastSeen.TryGetValue(ship, out float last), news = !before || _clock - last > NewsAgain; _lastSeen[ship] = float.MaxValue; if (!before) _closing[ship] = -1; if (!news) return; if (before && _breaker && _view.Ship(ship)?.Class.Small == false) { ComesBack(ship, last); return; }
        bool dearer = Dearer(ship); if (_clock - _justAt > 1.5f) _justSeen.Clear(); if (!_justSeen.Contains(ship)) _justSeen.Add(ship); _justAt = _clock; if (_sightLine != null) _news.RemoveAll(n => n.Text == _sightLine && _justSeen.Count > 1);
        _sighted.Add(_sightLine = InSight(_justSeen.Select(i => _log.Ships[i].Class))); Put(ship, _sightLine, false); bool breaks = _view.Ship(ship)?.Class.Small == false; if (_meets >= 0) { _meetsAt = _clock + Appears; if (breaks && !_breaker) _meets = ship; } // one more just before it stops: he is to stand there as well
        else if (!_contact) Contact(ship); else if (breaks && !_breaker || !before && Quarry(ship)) { Contact(ship); _again = true; } else if (dearer) { Contact(ship); _again = _dearer = _forWorth = true; } _breaker |= breaks;
    }
    /// <summary>The first of the ships he came for, to stop them or to burn them: the battle stops for it even if bigger guns were met before. In Night Shift the Tender came into sight with "Enemy Writ in sight" (the Admiral, 28 December, 22:22), and in Out of the Dust the Mandate slipped past behind its Decree and only a line of news said so (the critic of 27 December, 15:24).</summary>
    bool Quarry(int ship) => Duty != null && !Watching && !OnGuard && DutyIs is Rules.SpaceTaskKind.Escort or Rules.SpaceTaskKind.Raid && Duty.Ships.Contains(ship) && Duty.Ships.All(i => i == ship || !_lastSeen.ContainsKey(i));
    bool _dearer, _forWorth; readonly Dictionary<int, int> _worths = new(); // it has stopped for one that is worth much more than those before; it is about to; what every enemy is worth who was seen
    /// <summary>Once in a battle: worth at least half as much again as the dearest one seen before. The Barricade came into sight eight seconds after the stop for a Wasp, and only a line of news said so (the critic of 27 December; the Admiral, 04:49). rule: data SightDearerPercent</summary>
    bool Dearer(int ship) { if (_view.Ship(ship) is not { } s) return false; int before = _worths.Where(w => w.Key != ship).Select(w => w.Value).DefaultIfEmpty(0).Max(); _worths[ship] = s.Class.Worth; return !_dearer && _screen.SightDearerPercent > 0 && before > 0 && s.Class.Worth * 100 >= before * _screen.SightDearerPercent; }
    /// <summary>It was gone again before the battle stopped for it: the line names those who stay, or it would name this one twice when it comes back a moment later.</summary>
    void Unsay(int ship) { int at = _sightLine == null ? -1 : _news.FindIndex(n => n.Text == _sightLine); _justSeen.Remove(ship); if (at < 0 || Reads >= 0) return; /* a line under the pointer stays */ if (_justSeen.Count == 0) { _news.RemoveAt(at); _sightLine = null; } else _news[at] = _news[at] with { Ship = _news[at].Ship == ship ? _justSeen[^1] : _news[at].Ship, Text = _sightLine = InSight(_justSeen.Select(i => _log.Ships[i].Class)) }; if (_sightLine != null) _sighted.Add(_sightLine); }
    /// <summary>"Enemy Rake in sight", "2 enemy Wasps in sight", "Enemy Rake and 2 Wasps in sight": one alone comes first.</summary>
    static string InSight(IEnumerable<string> names) { string all = Counted(names.GroupBy(n => n).OrderBy(g => g.Count() > 1).SelectMany(g => g)); int gap = all.IndexOf(' '); return (char.IsDigit(all[0]) ? $"{all[..gap]} enemy{all[gap..]}" : "Enemy " + all) + " in sight"; }

    const float Appears = 0.9f; int _meets = -1; float _meetsAt; bool _breaker, _again; // seconds: the enemy has faded in when the battle stops; whether an enemy has been met that can break a shield
    /// <summary>The first enemy, and once more the first one that can break a shield, if those before it could not (65-first-fight-without-fighters, C8): it decides the fight, and it comes while everybody looks at the others.</summary>
    void Contact(int ship) { _contact = true; if (StopsAtContact && _stopsSight && _screen.StopAtFirstContact && _ready) (_meets, _meetsAt) = (ship, _clock + Appears); }

    Vector2? _restsAt; /// <summary>The battle has stopped by itself and the picture has moved under a pointer that rests: it points at a place nobody meant. Until the player moves it, or presses something, nothing shows what the next click would do (order 140).</summary>
    public bool Rests => _restsAt != null && _host.Paused;
    void Stirs(InputEvent e) { if (_restsAt is { } p && (e is InputEventMouseMotion m && m.Position.DistanceTo(p) > 3 || e is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true })) _restsAt = null; }

    float _stoppedAt = -9; const float MeansStop = 0.7f; /// <summary>For the checks and the films, which press the space bar to go on: there it goes on at once unless they ask.</summary>
    public bool? HoldsStop;
    /// <summary>The battle has just stopped by itself, for an enemy in sight or for a dying ship. Whoever presses the space bar in the same moment has seen the same thing and means "stop": for 0.7 s it does not start the clock again, however often (order 166: it cost the Admiral a Mandate). The same for a click on the clock.</summary>
    bool JustStopped => _host.Paused && _real - _stoppedAt < MeansStop && (HoldsStop ?? ByHand <= 0);

    /// <summary>In every picture until that enemy stands there: then the battle stops, and the camera shows him and all ships of the player.</summary>
    /* for the check: how long the search for that picture took, in thousandths of a second */ public float MeetMs { get; private set; }
    float _metAt = -9; const float AfterDying = 3; // when it stopped for an enemy in sight, in seconds of the picture; seconds of the battle after a stop for a dying ship
    void Meet()
    {
        if (_meets < 0 || _clock < _meetsAt) return; int ship = _meets; _meets = -1; bool worth = _forWorth; _forWorth = false; bool back = _back.Ship == ship; float saw = _back.Last; _back = (-1, 0); if (back && _view.Ship(ship) == null) { _lastSeen[ship] = saw; return; } /* gone again: the next time counts as its return */ if (_view.Ship(ship) == null) { if (worth) _dearer = false; else { _contact = _again; _breaker = false; } _lastSeen.Remove(ship); Unsay(ship); return; } // it is gone again: the next time counts as the first
        float free = Math.Max(_dyingStops > 0 ? _dyingAt + AfterDying : 0, _again ? _sightStop + _screen.SightApartMs / 1000f : 0); if (_clock < free && Quarry(ship)) { (_meets, _meetsAt, _forWorth) = (ship, free, worth); return; } // the ship he came for: its stop waits, it is not dropped. It flies beside its guard, and the stop was just for him
        if (_dyingStops > 0 && _clock - _dyingAt < AfterDying) { _dearer &= !worth; _closing.TryAdd(ship, -1); return; } // it has just stopped for a dying ship: the news line and the ring are enough
        if (_again && !back && _clock - _sightStop < _screen.SightApartMs / 1000f) { _dearer &= !worth; _closing.TryAdd(ship, -1); return; } // it has just stopped for another one, and he has pressed the space bar: news and a ring, and no second stop a second later (the critic of build 30, What the Hand Left at 0:51 and 0:52)
        if (!_host.Paused) { _metAt = _stoppedAt = _real; _host.Paused = true; string cls = _log.Ships[back ? ship : _justSeen.Append(ship).Where(i => _view.Ship(i) != null).OrderByDescending(i => _view.Ship(i).Class.Worth).First()].Class; int like = back ? 1 : _justSeen.Append(ship).Distinct().Count(i => _view.Ship(i) != null && _log.Ships[i].Class == cls); _stopFor = like > 1 ? $"{Counted(Enumerable.Repeat(cls, like))} are in sight. " /* "The Writ is in sight" stood beside the line "2 enemy Writs in sight" */ : $"The {cls} is {(back ? "back" : "in sight")}. "; (_sightStops, _sightOf) = (back ? "" : _stopFor, cls); /* of several the one that is worth most: "The Warrant is in sight", and a Mandate II stood beside it (the critic of 27 December) */ }
        _closing.TryAdd(ship, -1); /* whom the clock names has a ring close onto it, also when it was seen for a moment before */ if (!_again && !back) foreach (var s in _view.Ships) if (s.Side != Side) _closing.TryAdd(s.Id, -1); /* and at the first sight everybody who stands there: a Wasp of Thunderheads had its ring a moment before the stop, while nobody was looking */ _sightStop = _clock; double began = _host.Seconds; ShowAll(ship); MeetMs = (float)(_host.Seconds - began) * 1000; _restsAt = _mouse; _arrives = _real + SpaceEye.Takes * 0.8f; if (!Chased) _ours = !_eye.Follows; _goal = null; _width = 0; // from here on it is the game's, unless it goes with a ship already
    }

    readonly Dictionary<int, float> _closing = new(); float _arrives = -9; const float Closes = 0.7f, Dims = 0.25f, ClosesFrom = 4; // enemies seen for the first time, and since when a ring closes onto them (-1: not yet); when the camera is there; seconds, seconds, times the size of the ship's own ring
    /// <summary>For the check: the enemies a ring closes onto now, and how far it has come.</summary>
    public IReadOnlyDictionary<int, float> Closing => _closing.Where(c => c.Value >= 0).ToDictionary(c => c.Key, c => (_real - c.Value) / Closes);
    /// <summary>Once onto every enemy that is seen for the first time, as soon as it stands in the picture and the camera is still: a ring that closes from four times the size of its own, twice as bright (65-first-fight-without-fighters, C8).</summary>
    void CloseIn()
    {
        foreach (int ship in _closing.Keys.ToArray())
        {
            var s = _s.Ships[ship]; if (_view.Ship(ship) == null) { if (_closing[ship] >= 0) _closing.Remove(ship); continue; } if (_closing[ship] < 0) { if (_meets >= 0 || _real < _arrives || s.Shown < 0.3f || !InPicture(ship)) continue; _closing[ship] = _real; }
            float x = (_real - _closing[ship]) / Closes; if (x > 1 + Dims / Closes) { _closing.Remove(ship); continue; } float y = Math.Min(1, x); y = 1 - (1 - y) * (1 - y); _over.Circle(s.Flight.Place(_clock), s.Long * RingWide * Mathf.Lerp(ClosesFrom, 1, y), (Yours(ship) ? YourWay : Foe) * (2 * Math.Min(1, x * 5) * (x < 1 ? 1 : 1 - (x - 1) * Closes / Dims)), 3);
        }
    }

    // ---------------------------------------------------------------- how badly it is hurt

    readonly Dictionary<int, Rect2> _hurt = new();
    bool Hurt(int ship) => !Yours(ship) && _view.Ship(ship) is { } s && (s.Hull < s.Class.HullMilli || s.Shield < s.Class.ShieldMilli);
    /// <summary>How full the shield of a ship is: its ring closes and breaks up with it (70-the-battle-screen, C2).</summary>
    float FullShield(int ship) => _view?.Ship(ship) is { } s ? s.Class.ShieldMilli == 0 ? 0 : s.Shield / (float)s.Class.ShieldMilli : 1;
    /// <summary>One of theirs that waited in the Deep has come out this moment: where the picture does not show it, an arrow at the edge says so while its light is there and a moment longer, long enough to click on it (the critic of What the Hand Left; the Admiral: "a good idea").</summary>
    bool CameNow(int ship) => !Yours(ship) && !Watching && _log.Arrivals.Any(a => a.Ship == ship && _clock - a.At is >= 0 and < CameStays); public const float CameStays = 5; // seconds
    /// <summary>1 while it is news that this one came out of the Deep there, then it fades: like the words about it.</summary>
    float JustCame(Rules.MarkView m) => CameOutHere(m) && !InDock(m) ? Math.Clamp((ArrivalStays + m.Tick * SpaceLog.Tenth - _clock) / 3, 0, 1) : 0;
    const float Far1 = 30, Far0 = 24; // points a hull is long on the screen: from here on its icon fades in over the ring, there it is whole (70, C1)
    /// <summary>Far out the class icon stands over each ring: the whole battle can still be read when the hulls are a few points long.</summary>
    void DrawFar(Overlay on)
    {
        foreach (var s in _s.Ships)
        {
            if (!Here(s) || s.Shown <= 0) continue; float strong = Math.Clamp((Far1 - s.Long / Pixel()) / (Far1 - Far0), 0, 1) * s.Shown; if (strong <= 0) continue; var of = SpaceIcons.Class(_log.Ships[s.Index].Class, s.You ? "you" : "enemy"); var at = Screen(Lifted(s.Index)); float up = SpaceScene.SideRing(s) * Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)) / Pixel();
            // over the ring; where a name lies there, its own or another ship's, beside the ring or under it: the name was there first
            var half = of.GetSize() / 2; float wide = SpaceScene.SideRing(s) / Pixel(); var spots = new[] { new Vector2(0, -up - half.Y - 3), new Vector2(wide + half.X + 4, 0), new Vector2(-wide - half.X - 4, 0), new Vector2(0, up + half.Y + 3) }; Rect2 At(int i) => new Rect2((at + spots[i] - half).Round(), of.GetSize()); bool Free(int i) => !_nameBoxes.Any(o => o.Intersects(At(i))); int was = _farAt.GetValueOrDefault(s.Index), n = Free(was) && (was == 0 || !Free(0)) ? was : Array.FindIndex([0, 1, 2, 3], Free); if (n < 0) continue; _farAt[s.Index] = n;
            var box = At(n); if (Taken().Any(t => t.Intersects(box))) continue; on.DrawTextureRect(of, s.You ? box : new Rect2(box.Position, new Vector2(-box.Size.X, box.Size.Y)), false, new Color(1, 1, 1, strong));
        }
        // and where an enemy came out of the Deep, as long as that is news: the outline of a Wasp is eight points long, a stranger called it "tiny, dim" (the Skies lead's sheet of 27 December)
        _markIcons.Clear();
        foreach (var m in _view.Marks)
        {
            float drawn = _s.Ships[m.Id].Long / Pixel(); /* as long as its outline is drawn, not as its class is: at 65 of 100 the Rake of the first fight had no icon and its five Wasps had one each (the critic of 28 December) */ float strong = Math.Clamp((Far1 - drawn) / (Far1 - Far0), 0, 1) * JustCame(m) * 0.85f; if (strong <= 0 || _s.Ships[m.Id].Node.Visible) continue; var of = SpaceIcons.Class(m.Class.Name, "enemy"); var half = of.GetSize() / 2; var at = Screen(Place(m.Motion)); float up = drawn / 2 + half.Y + 4;
            foreach (var spot in new[] { new Vector2(0, -up), new Vector2(0, up), new Vector2(half.X + 10, 0), new Vector2(-half.X - 10, 0) }) { var box = new Rect2((at + spot - half).Round(), of.GetSize()); if (_nameBoxes.Any(o => o.Intersects(box)) || _texts.Any(t => Covers(t.At, t.Text, t.Middle).Intersects(box)) || Taken().Any(t => t.Intersects(box))) continue; on.DrawTextureRect(of, new Rect2(box.Position, new Vector2(-box.Size.X, box.Size.Y)), false, new Color(1, 1, 1, strong)); _markIcons[m.Id] = box; break; }
        }
    }
    readonly Dictionary<int, Rect2> _markIcons = new(); /// <summary>For the check: the enemies out of sight whose icon stands where they came out, and where it is; whom an order there means.</summary>
    public IReadOnlyDictionary<int, Rect2> MarkIcons => _markIcons; public int MarkUnder(Vector2 p) => MarkAt(p); public bool TooShort(int ship) => _s.Ships[ship].Long / Pixel() < Far0 && !InDock(_view.Marks.First(m => m.Id == ship)); public int[] Slipped => [.. _view.Marks.Where(Slips).Select(m => m.Id)];
    readonly Dictionary<int, int> _farAt = new(); // on which side of its ring the icon of a ship stands
    /// <summary>What the bars take beyond the name, in pixels of a picture 1,920 wide: the name looks for a place where both have room.</summary>
    float BarRoom(int ship) => Hurt(ship) ? 22 * Tall * 1920 / GetViewportRect().Size.X : 0;
    /// <summary>For the checks: the enemies whose bars stand in the picture and where, and those whose names do.</summary>
    public IReadOnlyDictionary<int, Rect2> Barred => _hurt; public readonly HashSet<int> BarsUnder = new(); /* their bars would lie under a part of the screen */ public int[] NamesSeen => _s.Names().Select(n => n.Ship).ToArray(); public IEnumerable<Rect2> Panelled => Taken();
    /// <summary>Under the name of every enemy that has lost hull or shield: two thin bars as in the list, the hull and the shield.</summary>
    void DrawHurt(Overlay on)
    {
        _hurt.Clear(); BarsUnder.Clear(); float k = Tall, wide = 62 * k; foreach (var (ship, spots, half, lit) in _s.Names())
        {
            if (!Hurt(ship) || _edge.Any(e => e.Ship == ship)) continue; var s = _view.Ship(ship); var mid = Screen(Mid(spots)); var ring = Screen(_s.Ships[ship].Flight.Place(_clock)); float to = half / Pixel() * Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)) + 6 * k; bool below = mid.Y > ring.Y; float lowest = spots.Max(p => Screen(new Vector3(p.X, 0, p.Y)).Y), highest = spots.Min(p => Screen(new Vector3(p.X, 0, p.Y)).Y); var at = new Vector2(mid.X - wide / 2, below ? lowest + to : highest - to - 10 * k).Round();
            if (_panes.Any(q => q.Holds && q.On && q.Box.Intersects(new Rect2(at, new Vector2(wide, 10 * k)))) || ClockWords.Grow(4 * k).Intersects(new Rect2(at, new Vector2(wide, 10 * k)))) { BarsUnder.Add(ship); continue; } // under a part of the screen nothing of it can be read, and across the words under the clock it strikes them out (the critic of 27 December)
            _hurt[ship] = new Rect2(at, new Vector2(wide, 10 * k)); Bars(on, at, wide, s.Hull / (float)s.Class.HullMilli, s.Class.ShieldMilli == 0 ? 0 : s.Shield / (float)s.Class.ShieldMilli, lit, false, s.WarmAt != 0); // they come and go with the name
        }
        static Vector3 Mid(Vector2[] spots) { var p = spots[spots.Length / 2]; return new Vector3(p.X, 0, p.Y); }
    }
    /// <summary>The two bars: hull or health, and below it, thinner, the shield in the colour of the side.</summary>
    readonly Dictionary<int, (float Cold, float At)> _coldRings = new(); const float Warms = 0.6f; // seconds: when a shield is warm its ring grows to its full width
    /// <summary>1: the shield is cold or getting warm (order 136): its ring is thin and dull. rule: m7-space-battle §12.12</summary>
    float ColdShield(int ship)
    {
        float to = _view?.Ship(ship) is { WarmAt: not 0, Class.ShieldMilli: > 0 } ? 1 : 0; if (!_coldRings.TryGetValue(ship, out var was)) { _coldRings[ship] = (to, _clock); return to; } float now = to > was.Cold ? to : Mathf.MoveToward(was.Cold, to, Math.Max(0, _clock - was.At) / Warms); _coldRings[ship] = (now, _clock); return now;
    }
    void Bars(Overlay on, Vector2 at, float wide, float hull, float shield, float lit, bool you, bool cold = false)
    {
        float k = Tall, point = GetWindow().Size.X / GetViewportRect().Size.X; float Half(float h) => MathF.Max(1, MathF.Round(h * k / 2 * point)) / point; float first = Half(5), gap = Half(4), second = Half(3); at.Y = MathF.Round((at.Y + (10 * k - first - gap - second) / 2) * point) / point; // half as thick, on whole pixels of the screen (Paul, 26 December, 21:15)
        on.DrawRect(new Rect2(at - Vector2.One * 2, new Vector2(wide + 4, first + gap + second + 4)), new Color(0, 0.01f, 0.02f, 0.75f * lit)); on.DrawRect(new Rect2(at, new Vector2(wide, first)), new Color(Look.Line, lit)); on.DrawRect(new Rect2(at, new Vector2(wide * hull, first)), new Color(hull < Weak1 ? Red : Look.Text, lit));
        var below = at + new Vector2(0, first + gap); on.DrawRect(new Rect2(below, new Vector2(wide, second)), new Color(Look.Line, lit)); on.DrawRect(new Rect2(below, new Vector2(wide * shield, second)), new Color((you ? Ui.You : Ui.Enemy).Lerp(Look.Dim, cold ? 0.55f : 0), lit)); // a cold one is dull here too (order 136)
    }
}
