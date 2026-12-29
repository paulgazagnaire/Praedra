using System;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Before the clock starts the one who was here first puts his ships where he wants them (70-the-battle-screen, D2): he drags them, behind a line. The ship itself hangs on the pointer and stands wherever the rules allow it next to that. rule: m7-space-battle §26
public partial class SpaceCommand
{
    int _puts = -1; (long X, long Y)? _putAt; string _putNot = ""; int _putTurn; bool _hasPut; const int TurnStep = 15; // the ship on the pointer, where it would stand, how far it was turned meanwhile (degrees); he has done it once in this battle
    /// <summary>The player's side was here first, and the clock has not started.</summary>
    public bool CanPlace => _ready && !Watching && !Opening && !_begun && !Over && _page == null && !Chased && _view.Tick == 0 && _view.Scene.Places == Side;
    /// <summary>For the checks: the ship that hangs on the pointer, or -1.</summary>
    public int Puts => _puts;
    /// <summary>Where that ship would stand if the button came up now; null: it goes back to where it was, and why.</summary>
    public (long X, long Y)? PutAt => _putAt; public string PutNot => _putNot;

    /// <summary>In every picture: the ship on the pointer, and the line it may not pass.</summary>
    void PlaceShips()
    {
        bool holds = CanPlace && _left && _drawn && _grip == Grip.Ship; if (!holds) { if (_puts >= 0 && (!CanPlace || _grip != Grip.Ship)) Back1(_puts); if (!CanPlace) return; }
        if (_view.Scene.Third is { } own) { float k = Mathf.DegToRad(Deg(own.Heading)); var mid = Place(own.X, own.Y); var along = new Vector3(MathF.Cos(k), 0, MathF.Sin(k)) * (own.HalfMm / 1000f); float px = Pixel(); _over.Dashes(mid - along, mid + along, Way * (holds ? 1 : 0.55f), 1.2f, 3 * px, 6 * px); }
        if (!holds) return; if (_puts >= 0 && _puts != _gripShip) Back1(_puts); _puts = _gripShip; Hang(); Stands(_puts, _putAt ?? PointedMm, Heading1(_puts)); _s.Ships[_puts].Thin = _putAt == null ? 0.42f : 1;
    }
    (long X, long Y) PointedMm => SpaceLog.Mm(Ground(_mouse) + _gripOff);
    void Hang()
    {
        var (x, y) = PointedMm; _putAt = _view.Scene.NearestPlace(_puts, x, y, _view.Data, Heading1(_puts)); if (_putAt != null) { _putNot = ""; return; } var (why, friend) = _view.Scene.WhyNot(_puts, x, y, _view.Data, Heading1(_puts));
        _putNot = why switch { Rules.NoPlace.OffTheField => "Outside the field", Rules.NoPlace.InTheRock => "In the rock", Rules.NoPlace.InItsDock => "It lies in its dock", Rules.NoPlace.NotYours => "Beyond your line", Rules.NoPlace.TooNear when friend >= 0 => $"Too close to the {_log.Ships[friend].Class}", _ => "No room here" };
    }
    /// <summary>It can fight: only such a ship stays chosen after it was put down.</summary>
    public bool HasGuns(int ship) => _view.Ship(ship)?.Class.LongReachMm > 0;
    static Vector3 Place(long x, long y) => SpaceLog.Place(x, y);
    int Heading1(int ship) => Rules.SpaceMath.Wrap(_view.Scene.Ships[ship].Heading + (long)_putTurn * Rules.SpaceMath.Degree);
    void Stands(int ship, (long X, long Y) at, int heading) => _s.Ships[ship].Flight.Stands(_log.Rows[ship][0] with { At = Place(at.X, at.Y), Nose = Deg(heading) });
    void Back1(int ship) { _puts = -1; _putAt = null; _putNot = ""; _putTurn = 0; _s.Ships[ship].Thin = 1; _s.Ships[ship].Flight.Stands(_log.Rows[ship][0]); }

    /// <summary>The button comes up: there it stands, and the battle begins from there.</summary>
    void PutDown()
    {
        if (_puts < 0) return; Hang(); int ship = _puts, heading = Heading1(ship); var at = _putAt; Back1(ship); if (!CanPlace || at is not { } p) return; var scene = _view.Scene; if (scene.Why(ship, p.X, p.Y, _view.Data, heading) != Rules.NoPlace.None) return;
        Stands(ship, p, heading); _hasPut = true; _host.Put(scene.Put(ship, p.X, p.Y, heading, _view.Data)); Choose([HasGuns(ship) ? ship : FirstShip()]); Did("place"); // a transport put down out of the way must not take the next click at an enemy: it flew at them alone (White Lie, the critic of 28 December)
    }
    /// <summary>The wheel, or the keys that turn the view, turn the ship on the pointer.</summary>
    bool TurnPut(int by) { if (_puts < 0) return false; _putTurn = (_putTurn + by * TurnStep) % 360; return true; }

    /// <summary>The words at the pointer while the ships are placed.</summary>
    (string, string, bool)? OnPlace()
    {
        if (!CanPlace) return null; if (_puts >= 0) return _putAt == null ? (_putNot, "it goes back", true) : ("Put it here", $"wheel or {TacticalLook.TurnKeys}: turn it", false);
        return !_left && _under >= 0 && Mine(_under) && !_hasPut && !Docked(_under) ? ("Drag it", "where it is to begin", false) : null;
    }
}
