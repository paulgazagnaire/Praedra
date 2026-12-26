using System;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// What the player hears of the battle (order 131): the ear knows no more than the eye. Every sound comes in the picture that shows what it belongs to, from the side it is on; the pause, the ride at the beginning and the card at the end are silent.
public partial class SpaceCommand
{
    SpaceSounds _sounds; public SpaceSounds Sounds => _sounds;

    /// <summary>Tells the sounds what has happened. A shooter nobody sees (-1) makes none.</summary>
    void Listen(Rules.SpaceEvent what, Rules.GunKind gun = default)
    {
        float at = what.Tick * SpaceLog.Tenth; switch (what)
        {
            case Rules.TurnFired { Ship: >= 0 } f: _sounds.Fires(f.Gun, at, f.Ship, SpaceLog.Place(f.FromX, f.FromY), _log.Units[f.Ship].Length); break;
            case Rules.TurnLanded { End: Rules.ShellEnd.Rock } r: _sounds.Hits(gun, r.End, at, -1, SpaceLog.Place(r.AtX, r.AtY), SpaceSounds.SmallShip); break;
            case Rules.TurnLanded { Hits: > 0 } l when Heard(l.Target): _sounds.Hits(gun, l.End, at, l.Target, LastAt(l.Target), _log.Units[l.Target].Length); break;
            case Rules.ShieldChanged s when Heard(s.Ship): Own(s.Up ? SpaceSounds.Of.ShieldUp : SpaceSounds.Of.ShieldDown, s.Ship); break;
            case Rules.ShipDestroyed d: Own(_log.IsCraft(d.Ship) ? SpaceSounds.Of.SquadronDestroyed : SpaceSounds.Of.ShipDestroyed, d.Ship); break;
            case Rules.ShipLeft g: Own(SpaceSounds.Of.ShipJumps, g.Ship); break;
        }
        void Own(SpaceSounds.Of of, int ship) => _sounds.Ship(of, at, ship, LastAt(ship), _log.Units[ship].Length);
        bool Heard(int ship) => ship >= 0 && _log.Rows[ship][^1] is { There: true, Seen: > 0 };
    }
    Vector3 LastAt(int unit) { var l = _log.Rows[unit]; for (int i = l.Count - 1; i >= 0; i--) if (l[i].There) return l[i].At; return _eye.Look; }

    Func<Vector3, (float, float)> _where;
    /// <summary>silent: the battle is being settled or has broken off, and what still sounds dies away.</summary>
    void Sound(float dt, bool silent = false) => _sounds.Step(dt, _clock, _host.Speed, silent || _host.Paused || Opening || Ended, _where);

    /// <summary>How much a place loses on the way to the camera, and how far to the side of the picture it is.</summary>
    (float Loss, float Pan) Heard1(Vector3 at)
    {
        var cam = _s.Cam; float across = _eye.Across * cam.Position.DistanceTo(at) / Math.Max(1, cam.Position.DistanceTo(_eye.Look)); var size = GetViewportRect().Size;
        if (cam.IsPositionBehind(at)) return (SpaceSounds.Loss(across, _eye.Whole.Across, true), Math.Sign((at - cam.Position).Dot(cam.Basis.X)));
        var p = cam.UnprojectPosition(at); return (SpaceSounds.Loss(across, _eye.Whole.Across, !new Rect2(Vector2.Zero, size).HasPoint(p)), Math.Clamp(p.X / size.X * 2 - 1, -1, 1));
    }

    /// <summary>The key: off, and back to what it was. The pointer says so for a moment.</summary>
    void SoundKey() { SpaceSounds.Toggle(); KeepShows(); _soundSaid = _real + SoundSays; }
    float _soundSaid = -1; const float SoundSays = 1.5f; // seconds
    (string, string, bool)? SoundWords() => _real > _soundSaid || _mouse.X < 0 ? null : (SpaceSounds.Choice == 0 ? "Sound off" : "Sound on", "", false);
}
