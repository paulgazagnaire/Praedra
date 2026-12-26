using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// A turret does not fire while a friend stands before its aim (order 162, sheet m7-space-battle §11.9). A gun that waits looks like a gun that sleeps, so the screen says why.
public sealed partial class SpaceCommand
{
    readonly Dictionary<(int Ship, int Battery), (float Since, float Last, string Mount, int Friend, int Target)> _hindered = new(); const float HeldFor = 0.5f, HeldAfter = 0.4f; // seconds: a friend who only flies past is no news, and a line does not blink with the ticks

    /// <summary>For each side of a chosen ship that waits for a friend: a broken line from the gun to the friend, a short bar where it stops, and the words beside it.</summary>
    void FriendLines()
    {
        foreach (int ship in _chosen)
        {
            if (_view.Ship(ship) is not { Waiting.IsDefaultOrEmpty: false, FriendInTheWay: >= 0 } s) continue; var c = s.Class;
            for (int b = 0; b < c.Batteries.Length; b++)
            {
                string mount = c.Batteries[b].Mounts.Select(m => c.Turrets[m].Id).FirstOrDefault(s.Waiting.Contains); if (mount == null || b >= s.Guns.Length || s.Guns[b].Target is not (>= 0 and var target)) continue;
                var old = _hindered.GetValueOrDefault((ship, b)); bool goes = old.Mount != null && _clock - old.Last < HeldAfter && old.Friend == s.FriendInTheWay; _hindered[(ship, b)] = (goes ? old.Since : _clock, _clock, goes ? old.Mount : mount, s.FriendInTheWay, target);
            }
        }
        var said = new HashSet<(int, int)>();
        foreach (var ((ship, battery), h) in _hindered.OrderBy(q => q.Key.Ship).ThenBy(q => q.Key.Battery).ToArray())
        {
            if (h.Last > _clock || _clock - h.Last > HeldAfter || !_chosen.Contains(ship) || _view.Ship(ship) is not { } s || _view.Ship(h.Friend) == null || !_log.IsCraft(h.Target) && _view.Ship(h.Target) == null) { _hindered.Remove((ship, battery)); continue; }
            if (h.Last - h.Since < HeldFor) continue; float lit = Math.Clamp((h.Last - h.Since - HeldFor) / 0.25f, 0, 1) * (1 - Math.Clamp((_clock - h.Last - 0.15f) / (HeldAfter - 0.15f), 0, 1));
            var t = s.Class.Turrets.First(q => q.Id == h.Mount); var pose = _s.Ships[ship].Flight.Pose(_clock); var from = Lifted(ship) + pose.Basis * new Vector3(t.AcrossMm / 1000f, 0, -t.AlongMm / 1000f); var to = _log.IsCraft(h.Target) ? LastAt(h.Target) : _s.Ships[h.Target].Flight.Place(_clock); var way = to - from; way.Y = 0; float far = way.Length(); if (far < 1) continue; way /= far;
            var friend = _s.Ships[h.Friend].Flight.Pose(_clock); var f = _log.Ships[h.Friend]; float stops = far; for (float x = 0; x < far; x += 25) { var q = friend.Basis.Orthonormalized().Transposed() * (from + way * x - friend.Origin); if (Math.Abs(q.X) < f.Width / 2 + 40 && Math.Abs(q.Z) < f.Length / 2 + 40) { stops = x; break; } }
            if (stops >= far) continue; var end = from + way * stops; var bar = new Vector3(-way.Z, 0, way.X) * (8 * Pixel()); _over.Dashes(from, end, YourWay * (0.8f * lit), 1.8f, 7, 6); _over.Line(end - bar, end + bar, YourWay * (1.3f * lit), 2.4f);
            if (said.Add((ship, h.Friend))) Say(Screen(end) + new Vector2(0, -12), "Friend in the way", Blue with { A = lit });
        }
    }
}
