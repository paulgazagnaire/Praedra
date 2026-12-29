using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The Admirals have faces (79-the-admiral-has-a-face): a small window with the portrait, the name and one line, and only when something happened to the ship they are aboard. The player's comes up over his list, the enemy's under the panel of the enemy.
// It changes nothing, it takes no click, and whoever misses it has missed nothing: what counts stands in the news. Who they are and what they say: Rules.SpaceLeaders. rule: m7-space-battle §28.5
public partial class SpaceCommand
{
    const float FaceStays = 4, FaceBeside = 3, FaceEvery = 20, FaceWaits = 4, GraveWaits = 15, FaceRests = 0.35f, FaceSettles = 0.3f, FaceMoves = 0.8f; // seconds of the player: a line; the player's own Admiral, once the camera has come to rest over his ships; from one line to the next; how long a line waits for its turn, and one that must not be missed; how long the pointer lies on the enemy's flagship; until the ride has begun, if there is one; so long a window that has just come up may still go somewhere else
    const float FaceHigh = LeaderArt.H, FaceGap = 12, FaceWide = 216, FaceStep = 36; // points: the window, from the face to the words, the words, from one place that is tried to the next
    static readonly string[] Star5 = ["...#...", "...#...", "#######", ".#####.", "..###..", ".##.##.", ".#...#."];

    Rules.SpaceLeaders _leaders; readonly string[] _admirals = ["", ""]; bool _faces = true; SpacePane _face; SpaceShade _faceShade;
    /// <summary>Who leads this side, as the player reads it; empty: nobody anybody has heard of.</summary>
    public string AdmiralOf(int side) => _admirals[side];
    /// <summary>For the checks: what the window says now, whose it is, and where it stands.</summary>
    public (int Side, string Line, Rect2 Box, bool Beside, bool Points, bool Grave)? FaceNow => _window is { } w && _face.On ? (w.Side, w.Line, _face.Box, w.Beside >= 0, w.Points, w.Grave) : null; public int FlagOf(int side) => Flag(side)?.Id ?? -1;

    /// <summary>A window that stands now. Beside: the ship it stands at, -1 = in the place of its side; Round: on which side of that ship. Points: for as long as the pointer lies on the flagship.</summary>
    sealed record Window1(int Side, string Line, float Until, Rect2 At, int Beside = -1, int Round = -1, bool Points = false, bool Grave = false);
    readonly record struct Wish(int Side, Rules.AdmiralMoment? Moment, string Line, float At, bool First = false) { public bool Grave => Moment is Rules.AdmiralMoment.Over or Rules.AdmiralMoment.Retreat; }
    Window1 _window; readonly List<Wish> _wishes = new(); readonly HashSet<(int, Rules.AdmiralMoment)> _spoken = new(); readonly bool[] _introduced = new bool[2]; int _spoke = -1; float _spokeAt = -99, _pointsAt; bool _began;

    /// <summary>Both sides' names, before the first picture.</summary>
    void Leaders(string data) { _leaders = Rules.SpaceLeaders.Load(data); (_admirals[0], _admirals[1]) = Choice?.Pair(_leaders) ?? _leaders.Pair(Setup); }
    void FacePane() { _face = new SpacePane(); AddChild(_faceShade = new SpaceShade(_face)); AddChild(_face); }
    Rules.ShipView Flag(int side) => _view.Ships.FirstOrDefault(s => s.Side == side && s.Flagship);

    // ---------------------------------------------------------------- what happens to them

    /// <summary>After every tick: what has happened to the ships of the two Admirals, as far as the player sees them.</summary>
    void Moments(IReadOnlyList<Rules.SpaceEvent> events)
    {
        if (Over) return; foreach (var m in events.OfType<Rules.FlagshipMoved>()) if (m.To >= 0 && _admirals[m.Side] != "" && _introduced[m.Side])
            { if (_view.Ship(m.To) is { Leaving: true } && events.OfType<Rules.ShipLeft>().Any(l => l.Ship == m.From)) continue; /* they all run, and the flagship was the first to jump: nobody has changed ships */ string ship = _log.Ships[m.To].Class; if (_ready) Put(m.To, $"{_admirals[m.Side]} goes over to the {ship}.", Yours(m.To)); Happens(m.Side, Rules.AdmiralMoment.Over, ship); }
        for (int side = 0; side < 2; side++)
        {
            if (_admirals[side] == "" || Flag(side) is not { } s) continue; bool new1 = !_introduced[side]; _introduced[side] = true; if (new1 && side != Side && _ready) _wishes.Add(new(side, null, Aboard(s), _real)); // seen for the first time
            if (s.Class.ShieldMilli > 0 && s.Shield == 0) Happens(side, Rules.AdmiralMoment.Shield, "", new1); if (s.Hull * 3 < s.Class.HullMilli) Happens(side, Rules.AdmiralMoment.Hull, "", new1);
            if (s.Leaving) { var all = _view.Ships.Where(o => o.Side == side).ToArray(); if (all.Count(o => o.Leaving) * 2 > all.Length) Happens(side, Rules.AdmiralMoment.Retreat, "", new1); } // a hurt flagship that leaves alone is no retreat
        }
    }
    static string Aboard(Rules.ShipView s) => $"Aboard the {s.Class.Name}.";
    /// <summary>Once in a battle for each of them. already: it was so when the player saw the ship first, and nothing has happened now.</summary>
    void Happens(int side, Rules.AdmiralMoment moment, string ship, bool already = false) { if (_spoken.Add((side, moment)) && !already && _ready && _leaders[_admirals[side]] is { } who) _wishes.Add(new(side, moment, who.Says(moment, ship), _real)); }

    // ---------------------------------------------------------------- the window

    /// <summary>In every picture: whether one stands, and whether the next one comes. One at a time, one every twenty seconds, and nobody twice in a row, but for whoever loses the ship or orders the retreat: that waits its turn and is said.</summary>
    void ShowFace(float dt, float points)
    {
        bool free = _faces && !Over && _page == null; if (!_began && !Opening && (_fleet.On || _films) && _real > FaceSettles) { _began = true; if (free && Opens && Fought <= 0 && (_view.Tick == 0 || Watching)) Begins(); }
        int on = _under >= 0 ? _under : _edgeOver; bool points1 = free && !Opening && !_films && on >= 0 && !Yours(on) && _view.Ship(on) is { Flagship: true } && _admirals[1 - Side] != ""; _pointsAt = points1 ? _pointsAt + dt : 0; if (_window is { Points: true } && !points1) _window = null;
        if (_window is { } w && (!free || _real > w.Until || w.Beside >= 0 && _begun)) _window = null;
        if (_window is { Beside: < 0 } stands && !Clear(stands.At, 0, false)) _window = stands.Until - _real > FaceStays - FaceMoves && PlaceOf(stands.Side, stands.Line) is { } other ? stands with { At = other } : null; // hardly there, and something comes: it looks for another place
        // the battle has stopped for an enemy and the camera has brought him under it: it goes where he is not, or goes away when there is no such place (an Ark that was back lay half under the words of Keth)
        if (_host.Paused && _waitsFor != "" && _window is { Beside: < 0 } over && Lies(over.At.Grow(FaceShade), false)) { if (PlaceOf(over.Side, over.Line) is { } free1 && !Lies(free1.Grow(FaceShade), false)) _window = over with { At = free1 }; else _window = null; }
        _wishes.RemoveAll(q => !_faces || Over || _real - q.At > (q.Grave ? GraveWaits : FaceWaits)); if (free && !Opening && _window == null)
        {
            if (_began) foreach (var q in _wishes.Where(q => (q.First || _real - _spokeAt >= FaceEvery) && (q.Grave || q.Moment == null || q.Side != _spoke)).OrderByDescending(q => q.Grave).ThenByDescending(q => q.Moment).ThenBy(q => q.Side != Side).ToArray())
                { if (PlaceOf(q.Side, q.Line) is not { } at) continue; _window = new(q.Side, q.Line, _real + FaceStays, at, Grave: q.Grave); _wishes.RemoveAll(o => o.Side == q.Side); if (!q.First || Watching) _spokeAt = _real; /* the Mandate he waited for, ten seconds before the first enemy: the face of that one's Admiral is not lost for it */ if (q.Moment != null) _spoke = q.Side; break; }
            if (_window == null && _pointsAt > FaceRests && Flag(1 - Side) is { } theirs && PlaceOf(1 - Side, Aboard(theirs)) is { } there) _window = new(1 - Side, Aboard(theirs), float.MaxValue, there, Points: true);
        }
        if (_window is { Beside: >= 0 } b) _window = BesideOf(b) is var (at, round) ? b with { At = at, Round = round } : b.At.HasArea() ? null : b; // the camera may move under it
        _face.Tell(!_nameless && _window is { } shown && shown.At.HasArea(), dt / 2, points, WriteFace); _faceShade.Lay(points);
    }
    /// <summary>The first window: his own Admiral beside the flagship. Whoever watches a battle that nobody leads sees both, one after the other, each in the place where they speak later.</summary>
    void Begins()
    {
        if (!Watching) { if (_admirals[Side] != "" && Flag(Side) is { } own) _window = new(Side, Aboard(own), _real + FaceBeside, default, own.Id); return; }
        _wishes.Clear(); foreach (int side in new[] { Side, 1 - Side }) if (_admirals[side] != "" && Flag(side) is { } s) _wishes.Add(new(side, null, Aboard(s), _real + (side == Side ? 0 : FaceStays), true));
    }
    static Vector2 SizeOf(string name, string line) => new(LeaderArt.W + FaceGap + Broken(line, FaceWide).Append(name).Max(l => SpacePane.Wide(l)), FaceHigh);

    /// <summary>The place of a side: the player's left, over his list; the enemy's right, under the panel that says who he is. Further from there when something lies in the way; null: nowhere now.</summary>
    const float FaceShade = 30; /* so far its shade is more than half dark */
    Rect2? PlaceOf(int side, string line)
    {
        var size = SizeOf(_admirals[side], line); bool own = side == Side; float x = own ? 16 : Wide.X - 40 - size.X, from = own ? (_fleet.On ? _fleet.Box.Position.Y : Wide.Y * 0.7f) - 10 - FaceHigh : 130, to = own ? _newsBox.End.Y + 12 : (_ship.On ? _ship.Box.Position.Y : Wide.Y * 0.8f) - 10 - FaceHigh;
        foreach (bool clear in new[] { true, false }) for (float y = from; own ? y >= to : y <= to; y += own ? -FaceStep : FaceStep) { var at = new Rect2(MathF.Round(x), MathF.Round(y), size); if (Clear(at, 8, false) && (!clear || !Lies(at.Grow(FaceShade), false))) return at; } return null; // not over an enemy either, if there is such a place
    }
    /// <summary>At the start it stands beside the ship itself, and stays on the side of it where it came up.</summary>
    (Rect2 At, int Round)? BesideOf(Window1 w)
    {
        var size = SizeOf(_admirals[w.Side], w.Line); var (mid, high) = Ring(_s.Ships[w.Beside]); float wide = high / Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)) + 18; high += 40; // its name stands over the ring, or under it
        Vector2[] round = [new(wide, -size.Y / 2), new(-wide - size.X, -size.Y / 2), new(-size.X / 2, -high - size.Y), new(wide * 0.6f, -high - size.Y), new(-wide * 0.6f - size.X, -high - size.Y), new(-size.X / 2, high)];
        foreach (bool clear in w.Round < 0 ? new[] { true, false } : [false]) for (int i = w.Round < 0 ? 0 : w.Round; i < (w.Round < 0 ? round.Length * 4 : w.Round + 1); i++) { var at = round[i % round.Length]; var box = new Rect2((mid + at + (at + size / 2).Normalized() * (i / round.Length * 40)).Round(), size); if (Clear(box, 0, true) && !(clear && Shaded(box))) return (box, i); } return null; // nor over another ship of his with its shade, if there is such a place: a Writ of The Canyon was half gone beside the words
        bool Shaded(Rect2 at) => _view.Ships.Where(s => s.Side == Side && s.Id != w.Beside).Any(s => { var (mid1, up) = Ring(_s.Ships[s.Id]); var half = new Vector2(up / Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)), up); return at.Grow(FaceShade).Intersects(new Rect2(mid1 - half, half * 2)); });
    }
    /// <summary>Nothing lies there that the player needs: none of his ships, not the pointer, nothing that is written, not the middle of the picture. more: so much more room than when it already stands.</summary>
    bool Clear(Rect2 at, float more, bool beside)
    {
        var frame = new Rect2(Vector2.Zero, Wide); if (!frame.Encloses(at) || at.Grow(more + 6).HasPoint(Pointer) || !beside && at.Intersects(new Rect2(Wide * 0.3f, Wide * 0.4f)) || Lies(at.Grow(more), true)) return false;
        return !Taken().Any(p => p.Intersects(at)) && !_panes.Any(p => p.On && p != _tag && p.Box.Intersects(at)) && !_edge.Any(e => e.Box.Intersects(at)) && !(_underClock.HasArea() && _underClock.Intersects(at));
    }
    /// <summary>A ship lies there, with the ring it stands in: one of the player's, or one of the enemy's.</summary>
    bool Lies(Rect2 at, bool own)
    {
        float flat = Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)); foreach (var s in _view.Ships) if (s.Side == Side == own) { var (mid, high) = Ring(_s.Ships[s.Id]); var half = new Vector2(high / flat, high); if (at.Intersects(new Rect2(mid - half, half * 2))) return true; } return false;
    }

    /// <summary>The face, and beside it the name and the line; the enemy's the other way round, at the right edge.</summary>
    void WriteFace(SpacePane p)
    {
        var w = _window; string name = _admirals[w.Side]; bool left = w.Beside >= 0 ? w.At.GetCenter().X >= Ring(_s.Ships[w.Beside]).Mid.X - 1 : w.Side == Side; var at = w.At; float x = left ? at.Position.X : at.End.X - LeaderArt.W, words = left ? x + LeaderArt.W + FaceGap : x - FaceGap; p.Picture(x, at.Position.Y, LeaderArt.For(name, LeaderArt.Setting.ShipWindow) as ImageTexture);
        var lines = Broken(w.Line, FaceWide).ToArray(); float y = at.Position.Y + MathF.Round((FaceHigh - 22 - 20 * lines.Length) / 2) - 1; p.Words(words, y, name, Bright, right: !left); y += 22; foreach (string line in lines) { p.Words(words, y, line, Look.Muted, right: !left); y += 20; }
        p.Box = at; float dark = at.Size.X - LeaderArt.W; p.Dark = new Rect2(left ? words - 8 : at.Position.X + 12, at.Position.Y + 14, Math.Max(20, dark - 16), FaceHigh - 28); p.Fades = new Vector4(left ? 20 : 60, 34, left ? 60 : 20, 34);
    }

    // ---------------------------------------------------------------- the star of the ship they are aboard

    /// <summary>The ship an Admiral with a name is aboard, as far as the player knows.</summary>
    public bool HasStar(int ship) => _view.Ship(ship) is { Flagship: true } s && _admirals[s.Side] != "";
    internal static void Star(SpacePane p, float x, float y, Color ink, string[] of = null) { of ??= Star5; for (int r = 0; r < of.Length; r++) for (int c = 0; c < of[r].Length; c++) if (of[r][c] == '#' && (c == 0 || of[r][c - 1] != '#')) { int long1 = 1; while (c + long1 < of[r].Length && of[r][c + long1] == '#') long1++; p.Fill(x + c, y + r, long1, 1, ink); } }
    /// <summary>Before the name on the field.</summary>
    void DrawStars(Overlay on)
    {
        foreach (var (ship, box) in _starAt) { var at = new Vector2(box.Position.X - 9, box.GetCenter().Y - 4).Round(); var ink = Yours(ship) ? Blue : Orange; if (HasStar(ship)) { Stamp(on, Star5, at, ink); at.X -= 11; } if (IsAbout(ship) && !Duty.OneCount /* there it stands with the clock, on the other side of the name */) { Stamp(on, About, at, ink); at.X -= 11; } }
        if (_skullAt is { } skull) Stamp(on, Skull, (skull - new Vector2(4, 4)).Round(), Alarm);
    }
    readonly List<(int Ship, Rect2 Box)> _starAt = new();
    void Stars() { _starAt.Clear(); LaySkull(); if (Over || Opening) return; foreach (var n in _s.Names()) if (n.Lit > 0.5f && (HasStar(n.Ship) || IsAbout(n.Ship)) && n.Spots.All(q => InFront(new Vector3(q.X, 0, q.Y))) && n.Spots.Any(q => Legible(new Vector3(q.X, 0, q.Y))) /* no star and no mark alone in the line under the clock or on a button, over a name that lies under it */) { var p = n.Spots.Select(q => Screen(new Vector3(q.X, 0, q.Y))).ToArray(); var box = new Rect2(p[0], Vector2.Zero); foreach (var q in p) box = box.Expand(q); _starAt.Add((n.Ship, box.Grow(n.Half / Pixel()))); } }

    /// <summary>On the card at the end: the Admiral of the side that has won, with a line.</summary>
    (string Name, string Line)? VictorOf(Rules.SpaceBattle ended) => _faces && ended.Result is { Winner: >= 0, Reason: Rules.SpaceEndReason.Task } taken && _called is { Last: not "" } called && taken.Winner != Duty?.Side && _admirals[taken.Winner] == called.By ? (called.By, called.Last) /* every name has been read */ : _faces && Rules.SpaceLeaders.AtTheEnd(ended) is { } moment && _leaders[_admirals[ended.Result.Winner]] is { } who ? (who.Name, who.Says(moment)) : null;
}
