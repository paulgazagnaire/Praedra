using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The player's camera (checks C1 to C4): from 2 km across the picture to the whole field, always at the same slant. Fingers move the picture at once, with a soft end of a fifth of a second; keys, buttons and a double click
/// start a move that is soft at both ends and takes about a second; then the picture stands still. It knows nothing of the battle but the place it is to follow.
/// </summary>
public sealed class SpaceEye
{
    public const float Nearest = 2000, Closest = 600, Fighting = 10000, Takes = 0.9f; // metres across, seconds: over one second is too long (the Admiral, 26 December, 14:25)
    const float Soft = 0.2f; // seconds until the picture has caught up with the fingers
    /// <summary>What the picture shows now: the place in its middle, metres across it there, degrees round the field.</summary>
    public Vector3 Look { get; private set; } public float Across { get; private set; } = Fighting; public float Turn { get; private set; }
    /// <summary>The view of the whole field; it depends on the shape of the window.</summary>
    public (Vector3 Look, float Across) Whole = (Vector3.Zero, 26000);
    Vector3 _look, _fromLook; float _across = Fighting, _turn, _fromAcross, _fromTurn, _t = 1, _takes = Takes, _arc; Func<Vector3?> _follow;

    public bool Follows => _follow != null;
    /// <summary>How wide the picture will be when the camera has arrived: three quick presses of + are three steps, not one.</summary>
    public float Wanted => _across; /* for the checks: the place it glides to */ public Vector3 Aims => _look;
    /// <summary>The way it will look when it has arrived, degrees.</summary>
    public float Turns => _turn;
    public bool Still => _t >= 1 && _follow == null && Look.DistanceTo(_look) < Across * 1e-4f && Math.Abs(Across - _across) < _across * 1e-4f && Math.Abs(Turn - _turn) < 0.01f;
    Vector3 Ahead => new(-Mathf.Sin(Mathf.DegToRad(_turn)), 0, -Mathf.Cos(Mathf.DegToRad(_turn)));
    Vector3 Right => new(Mathf.Cos(Mathf.DegToRad(_turn)), 0, -Mathf.Sin(Mathf.DegToRad(_turn)));

    /// <summary>There at once: the first picture of a battle.</summary>
    public void Set(Vector3 look, float across, float turn, float slant = SpaceLook.Slant) { _look = look; _across = across; _turn = turn; Keep(); Look = _look; Across = _across; Turn = _turn; _t = 1; _follow = null; Slant = _slant = slant; }

    /// <summary>Slides the view: metres to the right and away, as the picture lies. The player has taken over: it follows nobody any more.</summary>
    public void Slide(float right, float away) { Take(); _follow = null; _look += Right * right + Ahead * away; Keep(); }
    /// <summary>Closer (under 1) or farther. The place under the fingers stays under them.</summary>
    public void Zoom(float factor, Vector3? under) { Grab(); float before = _across; _across = Math.Clamp(_across * factor, Math.Min(Nearest, before), Whole.Across); if (_follow == null && under is Vector3 u) _look = u + (_look - u) * (_across / before); Keep(); }
    public void Spin(float degrees) { Grab(); _turn += degrees; }

    /// <summary>A move by key, button or double click. follow: it ends at a place that itself moves, and stays with it. near: the end of a battle may be looked at from nearer than a hand can go. arc: on the way it goes back by such a share, for a long way over the field.</summary>
    public void Go(Vector3? look = null, float? across = null, float turn = 0, Func<Vector3?> follow = null, float takes = Takes, bool near = false, float arc = 0, float slant = SpaceLook.Slant)
    {
        _slant = slant; _fromSlant = Slant; _takes = takes; _arc = arc; _drift = default; _widens = 0; _fromLook = Look; _fromAcross = Across; _fromTurn = Turn; _t = 0; if (follow != null) _follow = follow; else if (look != null) _follow = null; if (look is Vector3 l) _look = l; if (across is float a) _across = Math.Clamp(a, near ? Closest : Math.Min(Nearest, _across), Whole.Across); _turn += turn; if (follow == null) Keep();
    }
    /// <summary>It drifts there by itself, soft at both ends, for as long as this is called: quick is how fast, in 1 a second; it never goes faster than fastest, a share of the picture a second, coming nearer included. Nowhere to go: it comes to rest at once, but without a jerk.</summary>
    /// <summary>It stands still in this very picture: a button has gone down, and what lies under the pointer must still lie there when it comes up again. Braking took a tenth of a second, and a click without moving the pointer first landed 57 m beside its place (order 233).</summary>
    public void Halt() { _drift = default; _widens = 0; }
    public void Drift((Vector3 Look, float Across)? to, float quick, float fastest, float dt)
    {
        if (_t < 1 || _follow != null) return; float wide = MathF.Log(_across); const float Brakes = 0.1f, Fine = 0.02f; // seconds
        for (float left = dt; left > 0; left -= Fine)
        {
            float step = Math.Min(left, Fine); if (to is { } goal) { _drift += ((goal.Look - _look) * quick * quick - _drift * 2 * quick) * step; _widens += ((MathF.Log(goal.Across) - wide) * quick * quick - _widens * 2 * quick) * step; } else { float k = MathF.Exp(-step / Brakes); _drift *= k; _widens *= k; } float fast = _drift.Length() / MathF.Exp(wide) + Math.Abs(_widens); if (fast > fastest) { _drift *= fastest / fast; _widens *= fastest / fast; } _look += _drift * step; wide += _widens * step;
        }
        _across = Math.Min(MathF.Exp(wide), Whole.Across); Keep();
    }
    Vector3 _drift; float _widens; // metres a second, and its logarithm

    public void ShowWhole() => Go(Whole.Look, Whole.Across);

    /// <summary>Fingers during a move: they take the picture as it is. On the way to a ship that is followed they change only the end of the way, else the picture would jump there.</summary>
    void Grab() { if (_follow == null) Take(); }
    /// <summary>Degrees it looks down: always the same while a player leads, lower in a battle that nobody leads.</summary>
    public float Slant { get; private set; } = SpaceLook.Slant; /* for the checks: where it is going */ public float Heading => _slant; float _slant = SpaceLook.Slant, _fromSlant = SpaceLook.Slant;
    /// <summary>It stands where it is, follows nobody any more and comes up to its common height.</summary>
    public void Free() { Take(); _follow = null; _slant = SpaceLook.Slant; }
    /// <summary>It is on its way somewhere.</summary>
    public bool Rides => _t < 1;
    /// <summary>A click ends a ride: the picture stands where it is, unless it goes with a ship.</summary>
    public void Rest() => Grab();
    void Take() { if (_t < 1) { _t = 1; _look = Look; _across = Across; _turn = Turn; } }

    /// <summary>The field's, in metres.</summary>
    public float Radius = SpaceLook.FieldRadius;
    const float Past = 1500; // so many metres over the edge it may look: nobody runs into a wall
    /// <summary>It never gets lost: the wider the picture, the nearer its middle stays to the middle of the field.</summary>
    void Keep() => _look = Within(_look, _across);
    public Vector3 Within(Vector3 look, float across)
    {
        float wide = Math.Clamp((across - Fighting) / Math.Max(1, Whole.Across - Fighting), 0, 1), most = (Radius + Past) * (1 - wide); var middle = Whole.Look * wide; var off = look - middle; off.Y = 0; if (off.Length() > most) off = off.Normalized() * most; return middle + off;
    }

    public void Step(float dt)
    {
        if (_follow != null) { if (_follow() is Vector3 at) _look = at with { Y = 0 }; else _follow = null; }
        if (_t < 1)
        {
            _t = Math.Min(1, _t + dt / _takes); float x = SpaceDirector.Soft(_t); Look = _fromLook.Lerp(_look, x); Across = MathF.Exp(Mathf.Lerp(MathF.Log(_fromAcross), MathF.Log(_across), x)) * (1 + _arc * MathF.Sin(MathF.PI * x)); Turn = Mathf.Lerp(_fromTurn, _turn, x); Slant = Mathf.Lerp(_fromSlant, _slant, x); return;
        }
        float k = 1 - MathF.Exp(-dt * 4 / Soft); Look = _follow != null ? _look : Look.Lerp(_look, k); Across = Mathf.Lerp(Across, _across, k); Turn = Mathf.Lerp(Turn, _turn, k); Slant = Mathf.MoveToward(Slant, _slant, dt * 40);
        if (Look.DistanceTo(_look) < Across * 2e-5f) Look = _look; if (Math.Abs(Across - _across) < _across * 2e-5f) Across = _across; if (Math.Abs(Turn - _turn) < 0.002f) Turn = _turn; // then it stands dead still
    }
}
