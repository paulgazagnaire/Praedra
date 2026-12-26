using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// A battle that is over runs once more out of its record, led by the camera of order 95, both fleets in sight. There are two doors to it: "Watch it again" on the card at the end (69-the-big-night board, order 133) and "Watch" on the report of a battle of the campaign
// (78-the-campaign-fights 2, SpaceCommand.Watch). From the card it is a second screen on top of the first: that one leaves the tree and comes back as it was, with its card. From the report nothing stands behind it, and it ends on a card of its own.
// Nothing the battle has decided can be decided twice: whoever watches has no campaign, no file and no orders.
public partial class SpaceCommand
{
    /// <summary>This screen only shows a battle that is over; the rules it was fought with.</summary>
    public Rules.SpaceRecord Filmed; public Rules.SpaceData FoughtWith;
    SpaceCommand _from; // the battle this one shows, while it is out of the tree; null: he came from a report
    /// <summary>It runs, or its last ship is still looked after: no hand can do more than stop it. Its own card, if it has one, is a card like every other.</summary>
    bool FilmRuns => Filmed != null && _card is not { Visible: true };

    /// <summary>For the check: the film it is, or null.</summary>
    public SpaceRerun Film => _host?.Rerun;
    /// <summary>For the check: the battle the button on the card would show, or null.</summary>
    public Rules.SpaceBattle Watchable => _film?.Ended;

    // ---------------------------------------------------------------- from the card and back

    (Rules.SpaceRecord Of, Rules.SpaceBattle Ended, Rules.SpaceChase Chase)? _film;
    /// <summary>The record of this battle as a file of it would be read. False: it cannot be, so there is no button.</summary>
    bool Filmable(Rules.SpaceBattle ended, Rules.SpaceChase chase)
    {
        _film = null; try { var r = Rules.SpaceRecord.Of(ended.Record.Lines()); if (r.Whole && r.Ticks == ended.Tick && r.Fits(ended.Data)) _film = (r, ended, chase); } catch (FormatException e) { GD.PushWarning($"This battle cannot be shown again: {e.Message}"); } return _film != null;
    }

    void WatchAgain()
    {
        if (_film is not { } f || GetParent() is not { } home) return; int at = GetIndex();
        var film = new SpaceCommand { Setup = Setup, Seed = Seed, Start = Start, FoughtAt = FoughtAt, Choice = Choice == null ? null : Choice with { Watch = true }, Side = Side, Watching = true, Chase = f.Chase, Filmed = Rules.SpaceRecord.Of(f.Ended.Record.Lines()), FoughtWith = f.Ended.Data, ByHand = ByHand, Opens = false, StopsAtContact = false, _from = this };
        film.Leave += () => { film._from = null; home.RemoveChild(film); film.QueueFree(); home.AddChild(this); home.MoveChild(this, at); Return(); }; home.RemoveChild(this); home.AddChild(film); home.MoveChild(film, at);
    }
    /// <summary>Back from the film: what the picture had set on the window is set again.</summary>
    void Return() { GetViewport().Scaling3DScale = _s.Parts.Sharp; _latency = System.Runtime.GCSettings.LatencyMode; System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency; Shown(); GrabFocus(); Where(); }
    /// <summary>The game ends while somebody watches: the battle behind it goes too.</summary>
    void FreeBehind() { if (_from is { } from) { _from = null; from.QueueFree(); } }

    // ---------------------------------------------------------------- while it runs

    const float LineStays = 5, FilmTurns = 1.5f; const int Before1 = 30, BeforeFirst = 10, NotAgain = 20, ShellAgo = 50, ShellSoon = 30; // seconds the line at the bottom stays; as fast as this while nobody fires; ticks: so long before a moment it goes on, before the first shell; a moment that is nearer than this is the one he sees already; so long after the last shell it runs faster, so long before the next one no longer
    bool _wantsNext, _closes, _goesBack, _backAlready, _partsSaid; float _askedAt; SpacePane _filmPane; SpaceShade _filmShade;

    /// <summary>The way back takes a moment, because the field behind is laid out again: until then it is dark, and not a picture that stands still.</summary>
    void GoDark() { if (_dark != null) return; _drew = GetViewport().Disable3D; GetViewport().Disable3D = true; AddChild(_dark = new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore }); _dark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); }
    ColorRect _dark; bool _drew, _nameless; int _darkFor;
    /// <summary>For the check: it is dark, and nothing of names, rings and bars is on the picture.</summary>
    public bool Dark => _dark != null; public bool Nameless => _nameless && !_words.Visible && !_s.Rim.Visible && !_face.On;
    /// <summary>Names, rings, bars, the edge of the field and all that is written over it, in or out: for whoever records his battle.</summary>
    void Namely() { _s.Named(!_nameless); _s.Rim.Visible = _words.Visible = !_nameless; }

    /// <summary>Once this picture is done: nothing of it is left to be drawn then.</summary>
    void GoBack() { if (!_backAlready) Callable.From(() => Leave?.Invoke()).CallDeferred(); _backAlready = true; }
    /// <summary>Esc while it is made ready. The other thread is waited for, so that nothing of it is left behind.</summary>
    bool LeftEarly() { if (Filmed == null || !_goesBack) return false; GoDark(); if (_making is { IsCompleted: false }) return false; if (_making is { IsCompletedSuccessfully: true }) _host ??= _making.Result.Host; GoBack(); return true; }

    /// <summary>In every picture, before anything else moves.</summary>
    void RunFilm(float dt)
    {
        if (Filmed == null) return; if (_goesBack) { GoDark(); if (_darkFor++ > 0) GoBack(); return; } // the dark picture is on the screen before anything is taken away
        int now = _view.Tick; if (!Over) { float speed = FilmPace(dt); if (_host.Speed != speed) _host.Speed = speed; }
        if (!_partsSaid && _host.Rerun.All) { _partsSaid = true; if (_host.Rerun.PartsAt is int p) GD.PushWarning($"This battle shows itself differently from tick {p} on: it is not the one that was fought."); }
        if (!Over && RunsOut) { _goesBack = true; return; } // it parted from what is written down and is not decided where that one was: there is nothing more to show
        if (!_wantsNext) return; if (Over) { _wantsNext = false; if (_from != null) _goesBack = true; else _cardAt = Math.Min(_cardAt, _clock); return; }
        if (_host.Rerun.Next(now + Before1 + NotAgain) is { } m) Jump(m.Tick - (m.What == "first shells" ? BeforeFirst : Before1), m); else if (_host.Rerun.All) { if (now < _host.Rerun.Ticks - Before1) Jump(_host.Rerun.Ticks - Before1, null); } else { _host.Rerun.Hurries = true; return; } // the last moments of the battle, or it does not know yet
        _wantsNext = _host.Rerun.Hurries = false;
    }

    /// <summary>The last tick that is written down is on the picture, and nobody has won.</summary>
    bool RunsOut => _host.Rerun.All && _view.Tick >= _host.Rerun.Ticks && _view.Result == null;
    /// <summary>For films and checks: a tick is waited for, so that every picture has its own.</summary>
    void FilmByHand(float dt) { if (_host.Paused) return; _clock += dt * _host.Speed; while (_view.Tick * SpaceLog.Tenth <= _clock - SpaceLog.Tenth + 1e-4f && _view.Result == null && _host.Broken == null && !RunsOut) { int was = _view.Tick; _host.Rerun.Skip(was + 1); Take(); if (_view.Tick == was) System.Threading.Thread.Sleep(1); } }

    /// <summary>To this tick in one picture, and the camera stands there already.</summary>
    void Jump(int to, SpaceRerun.Moment? m)
    {
        if (!_begun || _host.Paused) TogglePause(); _host.Rerun.Skip(to); Take(); _clock = _s.Now = _view.Tick * SpaceLog.Tenth; _news.Clear(); if (m is not { } at || !ToSee(at.Ship)) { _films = false; return; }
        int with = at.With >= 0 && Lives(at.With) && at.What != "breaks" ? at.With : Scenes().Where(s => s.Ship == at.Ship && s.With >= 0).OrderByDescending(s => s.Worth).Select(s => s.With).FirstOrDefault(-1);
        Hands(); To(new Scene1(at.What == "breaks" ? "dying" : at.What, at.Ship, with, 100)); _eye.Step(60); // it does not ride there: the time has jumped as well
    }

    /// <summary>The battle is over once more: its last ship is looked after as it was then, and after that the card is there again.</summary>
    void CloseFilm() { if (!_closes) { _closes = true; Finale(); } else if (_clock >= _cardAt) _goesBack = true; }

    /// <summary>All that a hand can do here: stop it, the next moment, the names away, out. Everything else only shows the line again.</summary>
    void FilmHears(InputEvent e)
    {
        if (e is InputEventMouseMotion { Relative: var by } && by.LengthSquared() <= 4) return; if (e is InputEventKey { Pressed: true, Echo: false } k) switch (k.PhysicalKeycode == Key.None ? k.Keycode : k.PhysicalKeycode)
            {
                case Key.Escape: _goesBack = true; return;
                case Key.Space: if (_ready) TogglePause(); return;
                case Key.Right: _wantsNext = true; return;
            }
        if (_ready && e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.M }) { SoundKey(); return; } // by the letter, as in the battle
        if (_ready && e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.N }) { _nameless = !_nameless; _askedAt = _nameless ? -LineStays : _real; Namely(); return; }
        if (e is InputEventKey { Pressed: true } || !_nameless && e is InputEventMouse) _askedAt = _real;
    }

    void SayKeys(float dt)
    {
        if (Filmed == null) return; if (_filmPane == null) { _filmPane = new SpacePane(); AddChild(_filmShade = new SpaceShade(_filmPane)); AddChild(_filmPane); _askedAt = _real; } if (_nameless) Namely(); // a change of the picture's sharpness puts the rings back
        float points = GetWindow().Size.X / Math.Max(1, Wide.X); bool looks = _wantsNext && _host.Rerun.Hurries; string line = looks ? "Looking for the next big moment." : _nameless ? "N: the names again.  Esc: back." : "Space stops it.  Right arrow: the next big moment.  N: no names.  Esc: back."; _filmPane.Tell((looks && !_nameless || _real - _askedAt < LineStays) && !Over, dt, points, p => { var size = Wide; float mid = MathF.Round(size.X / 2), y = size.Y - 44, half = SpacePane.Wide(line) / 2; p.Words(mid, y, line, Look.Muted, middle: true); p.Box = new Rect2(mid - half, y, half * 2, 20); p.Dark = new Rect2(mid - half, y - 2, half * 2, 24); p.Fades = new Vector4(60, 24, 60, 24); }); _filmShade.Lay(points);
    }

    // ---------------------------------------------------------------- the player's own battle, kept in the list of the page before it

    SpaceKeptList _keeps;
    /// <summary>What the card says of it: null when this is no battle of his own, "" when it is not kept yet, else its name. The start belongs to it: another start of a kept battle is another battle. rule: 69-the-big-night board, order 138</summary>
    string KeptName() => Choice is not { Fight: SpaceChoice.Own } || Campaign != null || Chase != null || Filmed != null ? null : (_keeps ??= SpaceKeptList.Read()).Same(Choice, Start, _leaders)?.Name ?? "";
    void KeepIt() { if (KeptName() != "") return; _card.Kept = (_keeps = SpaceKeptList.Read()).Keep(Choice, Start, _host.Ended.Data, _leaders).Name; }
}
